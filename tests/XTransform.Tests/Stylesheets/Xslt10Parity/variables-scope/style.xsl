<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:variable name="total" select="sum(/library/book/price)"/>
<xsl:variable name="names"><xsl:for-each select="/library/book"><xsl:value-of select="author"/>,</xsl:for-each></xsl:variable>
<xsl:template match="/"><xsl:variable name="total" select="'shadow'"/><xsl:value-of select="$total"/>|<xsl:value-of select="$names"/>|<xsl:value-of select="string-length($names)"/>|<xsl:call-template name="g"/></xsl:template>
<xsl:template name="g"><xsl:value-of select="$total"/></xsl:template>
</xsl:stylesheet>
