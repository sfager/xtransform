<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:template match="book"><xsl:text>base:</xsl:text><xsl:value-of select="title"/><xsl:text>
</xsl:text></xsl:template>
<xsl:template match="book[@year='2005']" priority="5"><xsl:text>base-2005:</xsl:text><xsl:value-of select="title"/><xsl:text>
</xsl:text></xsl:template>
</xsl:stylesheet>
