<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="1 div 3"/>|<xsl:value-of select="100000000000000000000"/>|<xsl:value-of select="0.00001"/>|<xsl:value-of select="0 div 0"/>|<xsl:value-of select="0.1 + 0.2"/>|<xsl:value-of select="2 div 3 * 3"/></xsl:template>
</xsl:stylesheet>
