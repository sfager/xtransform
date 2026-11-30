<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="book"><xsl:text>book </xsl:text></xsl:template>
<xsl:template match="*"><xsl:text>star </xsl:text><xsl:apply-templates/></xsl:template>
<xsl:template match="library/book"><xsl:text>lib-book </xsl:text></xsl:template>
<xsl:template match="book[@year='2005']"><xsl:text>y2005 </xsl:text></xsl:template>
<xsl:template match="book[@id='b3']" priority="-1"><xsl:text>low </xsl:text></xsl:template>
<xsl:template match="title|price|author|tags|note" priority="0.5"><xsl:text>t </xsl:text></xsl:template>
<xsl:template match="text()"/>
</xsl:stylesheet>
